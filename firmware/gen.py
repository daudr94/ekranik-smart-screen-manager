# Petle, od ktorych zalezy szybkosc: po jednej wersji na kazda mozliwa nozke WR (P3.0 1 2 3 5)
o=['\t.module hot','\t.area CSEG (CODE)','P1 = 0x90']
for b in (0,1,2,3,5):
    wr='0x%02X'%(0xB0+b)
    st=lambda s:[f'\tmov P1,{s}',f'\tclr {wr}',f'\tsetb {wr}']
    o+=[f'\t.globl _rle{b}',f'_rle{b}:']+[f'd{b}$:' if 0 else f'dec{b}:','\tmovx a,@dptr','\tinc dptr',f'\tjz fin{b}',f'\tjb acc.7,run{b}','\tmov r7,a']
    o+=[f'lit{b}:','\tmovx a,@dptr','\tinc dptr']+st('a')+['\tmovx a,@dptr','\tinc dptr']+st('a')+[f'\tdjnz r7,lit{b}',f'\tsjmp dec{b}']
    o+=[f'run{b}:','\tanl a,#0x7f','\tmov r7,a','\tmovx a,@dptr','\tinc dptr','\tmov r5,a','\tmovx a,@dptr','\tinc dptr','\tmov r6,a']
    o+=[f'rl{b}:']+st('r5')+st('r6')+[f'\tdjnz r7,rl{b}',f'\tsjmp dec{b}',f'fin{b}:','\tret']
open('hot.asm','w').write('\n'.join(o)+'\n')
